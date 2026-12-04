pipeline {
  agent any

  options {
    timestamps()
    disableConcurrentBuilds()
    skipDefaultCheckout(true)
  }

  environment {
    SERVER_ENV_DIR = '/etc/django'
  }

  stages {
    stage('Checkout develop') {
      steps {
        script {
          if (env.BRANCH_NAME && env.BRANCH_NAME != 'develop') {
            error('Deployment only runs from the develop branch')
          }
        }
        checkout scm
        dir('NimbusRAG') {
          git branch: 'develop', url: 'https://github.com/qshuse/NimbusWorker.git'
        }
        dir('nimbus-web') {
          git branch: 'develop', url: 'https://github.com/qshuse/NimbusClient.git'
        }
      }
    }

    stage('Check server env files') {
      steps {
        sh '''
          test -r "$SERVER_ENV_DIR/chatbotai.compose.env"
          test -r "$SERVER_ENV_DIR/nimbusrag.lightrag.env"
          test -r "$SERVER_ENV_DIR/nimbusrag.worker.env"
          test -r "$SERVER_ENV_DIR/nimbus-web.env"
        '''
      }
    }

    stage('Start shared infrastructure') {
      steps {
        sh '''
          docker compose --env-file "$SERVER_ENV_DIR/chatbotai.compose.env" \
            up -d postgres minio rabbitmq
          docker network inspect nimbus_default >/dev/null
        '''
      }
    }

    stage('Build and start Nimbus API') {
      steps {
        sh '''
          docker compose --env-file "$SERVER_ENV_DIR/chatbotai.compose.env" \
            up -d --build api
        '''
      }
    }

    stage('Build and start LightRAG and worker') {
      steps {
        sh '''
          LIGHTRAG_ENV_FILE="$SERVER_ENV_DIR/nimbusrag.lightrag.env" WORKER_ENV_FILE="$SERVER_ENV_DIR/nimbusrag.worker.env" docker compose -f NimbusRAG/docker-compose.yml up -d --build
        '''
      }
    }

    stage('Build and start web') {
      steps {
        sh '''
          NIMBUS_WEB_ENV_FILE="$SERVER_ENV_DIR/nimbus-web.env" \
          docker compose -f nimbus-web/docker-compose.yml up -d --build
        '''
      }
    }

    stage('Deployment status') {
      steps {
        sh '''
          docker compose --env-file "$SERVER_ENV_DIR/chatbotai.compose.env" ps
          LIGHTRAG_ENV_FILE="$SERVER_ENV_DIR/nimbusrag.lightrag.env" WORKER_ENV_FILE="$SERVER_ENV_DIR/nimbusrag.worker.env" docker compose -f NimbusRAG/docker-compose.yml ps
          NIMBUS_WEB_ENV_FILE="$SERVER_ENV_DIR/nimbus-web.env" docker compose -f nimbus-web/docker-compose.yml ps
        '''
      }
    }
  }
}
