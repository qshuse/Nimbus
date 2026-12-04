pipeline {
  agent any

  options {
    timestamps()
    disableConcurrentBuilds()
  }

  triggers {
    pollSCM('H/1 * * * *')
  }

  environment {
    SERVER_ENV_DIR = '/etc/django'
    ASPNETCORE_ENVIRONMENT = 'Development'
  }

  stages {
    stage('Check deployment branch') {
      steps {
        script {
          if (env.BRANCH_NAME && env.BRANCH_NAME != 'develop') {
            error('Deployment only runs from the develop branch')
          }
        }
      }
    }

    stage('Checkout') {
      steps {
        checkout scm
      }
    }

    stage('Check server env') {
      steps {
        sh 'test -r "$SERVER_ENV_DIR/chatbotai.compose.env"'
      }
    }

    stage('Build and deploy Nimbus API') {
      steps {
        sh '''
          docker network inspect nimbus_default >/dev/null
          docker compose --env-file "$SERVER_ENV_DIR/chatbotai.compose.env" \
            up -d --build --no-deps api
        '''
      }
    }

    stage('Deployment status') {
      steps {
        sh 'docker compose --env-file "$SERVER_ENV_DIR/chatbotai.compose.env" ps api'
      }
    }
  }
}
